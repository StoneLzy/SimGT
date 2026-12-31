"""Offline checks with synthetic screens. Never connect to a device."""
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import numpy as np

import cycle


class Guards(unittest.TestCase):
    def test_regions(self):
        with tempfile.TemporaryDirectory() as folder:
            root=Path(folder)
            for kind, parts in cycle.PARTS.items():
                image=np.zeros((720,1280,3),dtype=np.uint8)
                cycle.enroll(root,kind,image)
                with self.assertRaises(FileExistsError):
                    cycle.enroll(root,kind,image)
                image[0:10]=255
                self.assertTrue(cycle.matches(root,kind,image))
                for x,y,r,b in parts:
                    changed=image.copy()
                    changed[y:b,x:r]=255
                    self.assertFalse(cycle.matches(root,kind,changed))

    def test_stops_on_mismatch(self):
        events=[]
        def check(ip,kind,*args):
            events.append(kind)
            if kind=="home":
                raise RuntimeError("unrecognized")
        with patch.object(cycle,"expect",check), patch.object(cycle,"request",
                lambda ip,cmd:events.append(cmd)), self.assertRaises(RuntimeError):
            cycle.leave("local","result")
        self.assertEqual(events,["connect","result","plus","home","disconnect"])

    def test_two_consecutive_matches(self):
        with patch.object(cycle,"request",return_value=b"x") as query, \
             patch.object(cycle,"picture"), patch.object(cycle.time,"sleep"), \
             patch.object(cycle,"matches",side_effect=[True,False,True,True]):
            cycle.expect("local","home")
            self.assertEqual(query.call_count,4)

    def test_batch_parks_once(self):
        from unittest.mock import call
        args=["cycle","192.168.1.10","--from-standby","--test","fleet","race","--park"]
        with patch("sys.argv",args), patch.object(cycle,"leave") as leave, \
             patch.object(cycle,"park") as park, patch.object(cycle.live,"run",side_effect=["a","b"]) as run:
            cycle.main()
            self.assertEqual(leave.call_args_list,[call(args[1],"standby"),call(args[1],"result","a"),
                                                    call(args[1],"result","b")])
            self.assertEqual(run.call_count,2)
            park.assert_called_once_with(args[1])

    def test_batch_stops_on_unrecognized_result(self):
        args=["cycle","192.168.1.10","--test","grid","race","--park"]
        with patch("sys.argv",args), patch.object(cycle,"expect"), patch.object(cycle,"park") as park, \
             patch.object(cycle,"leave",side_effect=RuntimeError("result")), patch.object(cycle.live,"run") as run:
            with self.assertRaises(RuntimeError): cycle.main()
            run.assert_called_once_with(args[1],"grid")
            park.assert_not_called()

    def test_timeout_does_not_repeat_input(self):
        commands=[]
        def action(ip,cmd):
            commands.append(cmd)
            if cmd=="plus": raise TimeoutError()
        with patch.object(cycle,"request",action), patch.object(cycle,"expect"), \
             self.assertRaises(TimeoutError):
            cycle.leave("local","standby")
        self.assertEqual(commands,["connect","plus","disconnect"])


if __name__=="__main__":
    unittest.main()
