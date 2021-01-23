using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;
using BMDSwitcherAPI;

namespace Mooseware.ClipRunner.AtemApi
{
    internal class AtemSwitcher
    {
		private readonly IBMDSwitcher switcher;

		public AtemSwitcher(IBMDSwitcher switcher)
		{
			this.switcher = switcher;
		}

		public IEnumerable<IBMDSwitcherMixEffectBlock> MixEffectBlocks
		{
			get
			{
				// Create a mix effect block iterator
				switcher.CreateIterator(typeof(IBMDSwitcherMixEffectBlockIterator).GUID, out IntPtr meIteratorPtr);
				if (!(Marshal.GetObjectForIUnknown(meIteratorPtr) is IBMDSwitcherMixEffectBlockIterator meIterator))
				{
					yield break;
				}

				// Iterate through all mix effect blocks
				while (true)
				{
					meIterator.Next(out IBMDSwitcherMixEffectBlock me);
					if (me != null)
					{
						yield return me;
					}
					else
					{
						yield break;
					}
				}
			}
		}

		public IEnumerable<IBMDSwitcherInput> SwitcherInputs
		{
			get
			{
				// Create an input iterator
				switcher.CreateIterator(typeof(IBMDSwitcherInputIterator).GUID, out IntPtr inputIteratorPtr);
				if (!(Marshal.GetObjectForIUnknown(inputIteratorPtr) is IBMDSwitcherInputIterator inputIterator))
				{
					yield break;
				}
				// Scan through all inputs
				while (true)
				{
                    inputIterator.Next(out IBMDSwitcherInput input);
                    if (input != null)
                    {
                        yield return input;
                    }
                    else
                    {
                        yield break;
                    }
                }
            }
        }
    }
}

